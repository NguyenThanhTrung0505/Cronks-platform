import { pages, type Path, type User } from './access'
export default function PendingPage({ path }: { path: Path; user: User }) {
  return (
    <section className="panel">
      <h1>{pages[path][0]}</h1>
      <p className="mt-3">Tính năng này chưa có dữ liệu từ máy chủ.</p>
    </section>
  )
}
